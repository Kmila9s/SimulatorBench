-- Ejerce: for sobre una variable acumuladora que cuenta los unos de una palabra de 16 bits (popcount registrado).
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity vl_popcount16 is
  port (
    clk  : in  std_logic;
    din  : in  std_logic_vector(15 downto 0);
    ones : out std_logic_vector(4 downto 0)
  );
end entity vl_popcount16;

architecture rtl of vl_popcount16 is
begin
  process (clk)
    variable cnt : unsigned(4 downto 0);
  begin
    if rising_edge(clk) then
      cnt := (others => '0');
      for i in din'range loop
        if din(i) = '1' then
          cnt := cnt + 1;
        end if;
      end loop;
      ones <= std_logic_vector(cnt);
    end if;
  end process;
end architecture rtl;
