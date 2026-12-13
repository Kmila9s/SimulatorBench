-- Ejerce: banco de 8 registros de 8 bits con escritura sincrona y lectura asincrona concurrente (rdata <= mem(to_integer(raddr))).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity arm_regfile8x8 is
  port (
    clk   : in  std_logic;
    we    : in  std_logic;
    waddr : in  std_logic_vector(2 downto 0);
    wdata : in  std_logic_vector(7 downto 0);
    raddr : in  std_logic_vector(2 downto 0);
    rdata : out std_logic_vector(7 downto 0)
  );
end entity arm_regfile8x8;

architecture rtl of arm_regfile8x8 is
  type mem_t is array (0 to 7) of std_logic_vector(7 downto 0);
  signal mem : mem_t := (others => (others => '0'));
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if we = '1' then
        mem(to_integer(unsigned(waddr))) <= wdata;
      end if;
    end if;
  end process;

  rdata <= mem(to_integer(unsigned(raddr)));
end architecture rtl;
