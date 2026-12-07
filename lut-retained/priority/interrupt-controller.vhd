-- Ejerce: controlador de 8 interrupciones con registros de pendientes y mascara, deteccion de flanco y seleccion de vector por cadena if/elsif de prioridad fija.
library ieee;
use ieee.std_logic_1164.all;

entity pr_irq_ctrl is
  port (
    clk      : in  std_logic;
    rst      : in  std_logic;
    irq      : in  std_logic_vector(7 downto 0);
    mask_we  : in  std_logic;
    mask_in  : in  std_logic_vector(7 downto 0);
    ack      : in  std_logic;
    int_req  : out std_logic;
    vector   : out std_logic_vector(2 downto 0)
  );
end entity pr_irq_ctrl;

architecture rtl of pr_irq_ctrl is
  signal irq_d   : std_logic_vector(7 downto 0) := (others => '0');
  signal pending : std_logic_vector(7 downto 0) := (others => '0');
  signal mask    : std_logic_vector(7 downto 0) := (others => '0');
  signal active  : std_logic_vector(7 downto 0);
  signal vec     : std_logic_vector(2 downto 0);
  signal any     : std_logic;
begin
  active <= pending and mask;

  process (all)
  begin
    any <= '1';
    if active(0) = '1' then
      vec <= "000";
    elsif active(1) = '1' then
      vec <= "001";
    elsif active(2) = '1' then
      vec <= "010";
    elsif active(3) = '1' then
      vec <= "011";
    elsif active(4) = '1' then
      vec <= "100";
    elsif active(5) = '1' then
      vec <= "101";
    elsif active(6) = '1' then
      vec <= "110";
    elsif active(7) = '1' then
      vec <= "111";
    else
      vec <= "000";
      any <= '0';
    end if;
  end process;

  process (clk)
    variable next_p : std_logic_vector(7 downto 0);
  begin
    if rising_edge(clk) then
      if rst = '1' then
        irq_d   <= (others => '0');
        pending <= (others => '0');
        mask    <= (others => '0');
      else
        irq_d  <= irq;
        next_p := pending or (irq and not irq_d);
        if ack = '1' and any = '1' then
          case vec is
            when "000"  => next_p(0) := '0';
            when "001"  => next_p(1) := '0';
            when "010"  => next_p(2) := '0';
            when "011"  => next_p(3) := '0';
            when "100"  => next_p(4) := '0';
            when "101"  => next_p(5) := '0';
            when "110"  => next_p(6) := '0';
            when others => next_p(7) := '0';
          end case;
        end if;
        pending <= next_p;
        if mask_we = '1' then
          mask <= mask_in;
        end if;
      end if;
    end if;
  end process;

  int_req <= any;
  vector  <= vec;
end architecture rtl;
